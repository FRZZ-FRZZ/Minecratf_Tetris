using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 下雪天气：仿 MC 的 snowing 标志 + snowLevel 渐变 + 雪花粒子视觉。
/// 计时与 <see cref="WeatherRainRuntime"/> / <see cref="WeatherThunderRuntime"/> 独立。
/// </summary>
[AddComponentMenu("Tetris/Weather Snow Runtime")]
[DisallowMultipleComponent]
[DefaultExecutionOrder(50)]
public sealed class WeatherSnowRuntime : MonoBehaviour
{
    public const float DefaultVisualThreshold = 0.2f;

    [Header("调试")]
    [ChineseLabel("强制雪天")]
    [SerializeField] private bool forceSnow;

    [ChineseLabel("强制强度")]
    [SerializeField, Range(0f, 1f)] private float forceIntensity = 1f;

    [ChineseLabel("切换快捷键")]
    [Tooltip("调试：立刻切换下雪标志，并重置雪时段计时")]
    [SerializeField] private KeyCode toggleKey = KeyCode.Y;

    [Header("雪循环")]
    [ChineseLabel("启用雪循环")]
    [Tooltip("仿 MC 天气计时：到期翻转 snowing，并重抽时长")]
    [SerializeField] private bool cycleEnabled = true;

    [ChineseLabel("晴最短(秒)")]
    [SerializeField, Min(1f)] private float clearDurationMin = 90f;

    [ChineseLabel("晴最长(秒)")]
    [SerializeField, Min(1f)] private float clearDurationMax = 300f;

    [ChineseLabel("雪最短(秒)")]
    [SerializeField, Min(1f)] private float snowDurationMin = 45f;

    [ChineseLabel("雪最长(秒)")]
    [SerializeField, Min(1f)] private float snowDurationMax = 120f;

    [Header("雪强渐变")]
    [ChineseLabel("渐变时长(秒)")]
    [SerializeField, Min(0.1f)] private float fadeSeconds = 5f;

    [ChineseLabel("雪可见阈值")]
    [SerializeField, Range(0f, 1f)] private float visualThreshold = DefaultVisualThreshold;

    [Header("雪花自定义")]
    [ChineseLabel("雪花大小")]
    [Tooltip("单片雪花边长（世界单位）")]
    [SerializeField, Min(0.01f)] private float snowflakeSize = 0.33f;

    [ChineseLabel("雪花量")]
    [Tooltip("1=默认量；越大雪花越多（同时影响生成速度与上限）")]
    [SerializeField, Min(0f)] private float snowflakeAmount = 1f;

    [ChineseLabel("棋盘减雪")]
    [Tooltip("开启后，棋盘区域内按下方比例显示雪花")]
    [SerializeField] private bool boardSnowCullEnabled = true;

    [ChineseLabel("棋盘雪花可见比例")]
    [Tooltip("1=棋盘上全显示，0.5=只显示一半，0=棋盘上不显示")]
    [SerializeField, Range(0f, 1f)] private float boardSnowVisibleRatio = 0.5f;

    [Header("结冰")]
    [ChineseLabel("启用结冰")]
    [Tooltip("雪可见时：本列最上方完整池水且正上方露空 → 变为冰块")]
    [SerializeField] private bool freezeEnabled = true;

    [ChineseLabel("冰块贴图")]
    [SerializeField] private Sprite iceSprite;

    [ChineseLabel("扫描间隔(秒)")]
    [SerializeField, Min(0.05f)] private float freezeScanInterval = 0.5f;

    [ChineseLabel("水锁定后免检(秒)")]
    [Tooltip("水方块锁定后这段时间内不扫描结冰")]
    [SerializeField, Min(0f)] private float freezeSuppressAfterWaterLock = 2f;

    [Header("积雪贴图")]
    [ChineseLabel("积雪草贴图")]
    [Tooltip("雪可见且土上方无方块时，将该土显示为草积雪贴图")]
    [SerializeField] private Sprite snowGrassSprite;

    [ChineseLabel("积雪树叶贴图")]
    [Tooltip("雪可见时，全盘普通树叶（不含樱花树叶）切换为此贴图")]
    [SerializeField] private Sprite snowLeafSprite;

    [ChineseLabel("草积雪最短延迟(秒)")]
    [Tooltip("露天土变为积雪草前的最短等待")]
    [SerializeField, Min(0f)] private float snowGrassDelayMin = 0.5f;

    [ChineseLabel("草积雪最长延迟(秒)")]
    [Tooltip("露天土变为积雪草前的最长等待；每格独立随机")]
    [SerializeField, Min(0f)] private float snowGrassDelayMax = 3f;

    [ChineseLabel("积雪消退最短延迟(秒)")]
    [Tooltip("雪结束后，积雪贴图恢复原贴图的最短等待")]
    [SerializeField, Min(0f)] private float snowThawDelayMin = 0.5f;

    [ChineseLabel("积雪消退最长延迟(秒)")]
    [Tooltip("雪结束后恢复原贴图的最长等待；每格独立随机")]
    [SerializeField, Min(0f)] private float snowThawDelayMax = 3f;

    [Header("引用")]
    [ChineseLabel("棋盘边框")]
    [SerializeField] private TetrisBoardBorder boardBorder;

    [ChineseLabel("雪视觉")]
    [SerializeField] private BoardSnowVisual snowVisual;

    [ChineseLabel("棋盘")]
    [SerializeField] private TetrisBoard board;

    private bool _wantSnow;
    private float _snowLevel;
    private float _timeRemaining;
    private bool _cycleInited;
    private float _freezeScanRemain;
    private float _freezeSuppressRemain;
    private TetrisBoard _subscribedBoard;
    private bool _snowCoverApplied;
    private bool _snowThawing;
    private bool _cycleSuppressedByExclusive;
    private readonly Dictionary<long, float> _snowGrassPending = new Dictionary<long, float>();
    private readonly HashSet<long> _snowGrassReady = new HashSet<long>();
    private readonly HashSet<long> _snowLeafReady = new HashSet<long>();
    private readonly Dictionary<long, float> _snowThawPending = new Dictionary<long, float>();
    private readonly List<long> _snowCoverScratch = new List<long>();
    private readonly HashSet<long> _snowGrassEligibleScratch = new HashSet<long>();

    /// <summary>下雪标志（强制或循环）。</summary>
    public bool WantSnow => forceSnow || _wantSnow;

    public float SnowLevel => _snowLevel;
    public bool IsVisuallySnowing => _snowLevel > visualThreshold;
    public float VisualThreshold => visualThreshold;
    public bool CycleEnabled => cycleEnabled;
    public bool ForceSnow => forceSnow;
    public float SnowDurationMin => snowDurationMin;
    public float SnowDurationMax => snowDurationMax;

    public void SetCycleSuppressedByExclusive(bool suppressed) =>
        _cycleSuppressedByExclusive = suppressed;

    /// <summary>调试：立刻抬高雪强，不等渐变。</summary>
    public void SnapSnowLevel(float level)
    {
        _snowLevel = Mathf.Clamp01(level);
        EnsureVisual();
        if (snowVisual != null)
        {
            snowVisual.SetSnowflakeSize(snowflakeSize);
            snowVisual.SetSnowflakeAmount(snowflakeAmount);
            snowVisual.SetBoardSnowCull(boardSnowCullEnabled, boardSnowVisibleRatio);
            snowVisual.SetSnowLevel(_snowLevel, visualThreshold);
        }
    }

    public static WeatherSnowRuntime EnsureOn(GameObject host, TetrisBoardBorder border = null)
    {
        if (host == null)
            return null;

        var snow = host.GetComponentInChildren<WeatherSnowRuntime>(true);
        if (snow == null)
            snow = host.AddComponent<WeatherSnowRuntime>();
        snow.ResolveBorder(border);
        snow.EnsureVisual();
        return snow;
    }

    public void ResolveBorder(TetrisBoardBorder preferred)
    {
        if (preferred != null)
            boardBorder = preferred;
        if (boardBorder == null)
            boardBorder = FindObjectOfType<TetrisBoardBorder>();
    }

    public void SetWantSnow(bool snowing)
    {
        if (_wantSnow == snowing)
            return;
        _wantSnow = snowing;
        if (cycleEnabled)
            _timeRemaining = RollDurationSeconds(snowing);
    }

    public void ToggleSnow()
    {
        if (!MoreSettingsStore.DebugKeys)
            return;

        WeatherRuntime weather = GetComponent<WeatherRuntime>();
        if (weather == null)
            weather = FindObjectOfType<WeatherRuntime>();
        if (weather != null && weather.ExclusiveWeatherEnabled)
        {
            weather.ToggleExclusiveKind(WeatherRuntime.ExclusiveWeatherKind.Snow);
            return;
        }

        if (!MoreSettingsStore.WeatherEffects)
            return;

        SetWantSnow(!_wantSnow);
    }

    private void Awake()
    {
        ResolveBorder(boardBorder);
        EnsureVisual();
        EnsureCycleStarted();
        ResolveBoard();
        BindBoardEvents();
    }

    private void OnEnable()
    {
        ResolveBorder(boardBorder);
        EnsureVisual();
        EnsureCycleStarted();
        ResolveBoard();
        BindBoardEvents();
    }

    private void OnDisable()
    {
        ForceClearSnowCover();
        UnbindBoardEvents();
    }

    private void OnValidate()
    {
        fadeSeconds = Mathf.Max(0.1f, fadeSeconds);
        forceIntensity = Mathf.Clamp01(forceIntensity);
        visualThreshold = Mathf.Clamp01(visualThreshold);
        clearDurationMin = Mathf.Max(1f, clearDurationMin);
        clearDurationMax = Mathf.Max(clearDurationMin, clearDurationMax);
        snowDurationMin = Mathf.Max(1f, snowDurationMin);
        snowDurationMax = Mathf.Max(snowDurationMin, snowDurationMax);
        snowflakeSize = Mathf.Max(0.01f, snowflakeSize);
        snowflakeAmount = Mathf.Max(0f, snowflakeAmount);
        boardSnowVisibleRatio = Mathf.Clamp01(boardSnowVisibleRatio);
        freezeScanInterval = Mathf.Max(0.05f, freezeScanInterval);
        freezeSuppressAfterWaterLock = Mathf.Max(0f, freezeSuppressAfterWaterLock);
        snowGrassDelayMin = Mathf.Max(0f, snowGrassDelayMin);
        snowGrassDelayMax = Mathf.Max(snowGrassDelayMin, snowGrassDelayMax);
        snowThawDelayMin = Mathf.Max(0f, snowThawDelayMin);
        snowThawDelayMax = Mathf.Max(snowThawDelayMin, snowThawDelayMax);
    }

    private void Update()
    {
        if (GameplayClock.Instance != null && GameplayClock.Instance.IsFocusPaused)
            return;

        if (MoreSettingsStore.DebugKeys &&
            toggleKey != KeyCode.None &&
            Input.GetKeyDown(toggleKey))
            ToggleSnow();

        TickCycle();

        float target = WantSnow ? (forceSnow ? Mathf.Clamp01(forceIntensity) : 1f) : 0f;
        if (forceSnow && _snowLevel < target)
            _snowLevel = target;
        else
        {
            float rate = 1f / Mathf.Max(0.1f, fadeSeconds);
            _snowLevel = Mathf.MoveTowards(_snowLevel, target, rate * Time.deltaTime);
        }

        EnsureVisual();
        if (snowVisual != null)
        {
            snowVisual.enabled = true;
            snowVisual.SetSnowflakeSize(snowflakeSize);
            snowVisual.SetSnowflakeAmount(snowflakeAmount);
            snowVisual.SetBoardSnowCull(boardSnowCullEnabled, boardSnowVisibleRatio);
            snowVisual.SetSnowLevel(_snowLevel, visualThreshold);
        }

        TickFreeze();
    }

    private void LateUpdate()
    {
        // 在棋盘其它视觉刷新之后再盖积雪，避免被顶面逻辑刷回
        TickSnowCover();
    }

    private void TickSnowCover()
    {
        ResolveBoard();
        BindBoardEvents();
        if (board == null)
            return;

        bool wantCover = IsVisuallySnowing &&
                         (snowGrassSprite != null || snowLeafSprite != null);

        if (wantCover)
        {
            // 雪再来时取消消退，已积雪格继续保持
            _snowThawing = false;
            _snowThawPending.Clear();
            TickSnowCoverAccumulate();
            board.ApplySnowCoverVisuals(
                snowGrassSprite,
                snowLeafSprite,
                _snowGrassReady,
                _snowLeafReady);
            _snowCoverApplied = _snowGrassReady.Count > 0 || _snowLeafReady.Count > 0;
            return;
        }

        if (_snowGrassReady.Count == 0 &&
            _snowLeafReady.Count == 0 &&
            !_snowThawing)
        {
            _snowGrassPending.Clear();
            if (_snowCoverApplied)
            {
                board.ClearSnowCoverVisuals();
                _snowCoverApplied = false;
            }

            return;
        }

        BeginSnowThawIfNeeded();
        TickSnowThaw();

        if (_snowGrassReady.Count > 0 || _snowLeafReady.Count > 0)
        {
            board.ApplySnowCoverVisuals(
                snowGrassSprite,
                snowLeafSprite,
                _snowGrassReady,
                _snowLeafReady);
            _snowCoverApplied = true;
            return;
        }

        board.ClearSnowCoverVisuals();
        _snowCoverApplied = false;
        _snowThawing = false;
        _snowThawPending.Clear();
        _snowGrassPending.Clear();
    }

    private void TickSnowCoverAccumulate()
    {
        int w = board.Width;
        int h = board.Height;

        if (snowLeafSprite != null)
        {
            for (int x = 0; x < w; x++)
            {
                for (int y = 0; y < h; y++)
                {
                    if (!board.IsSnowCoverableLeafCell(x, y))
                        continue;

                    _snowLeafReady.Add(TetrisBoard.MakeCellKey(x, y));
                }
            }
        }

        if (snowGrassSprite == null)
        {
            _snowGrassPending.Clear();
            return;
        }

        _snowGrassEligibleScratch.Clear();
        for (int x = 0; x < w; x++)
        {
            for (int y = 0; y < h; y++)
            {
                if (!board.HasEffectTag(x, y, PieceShape.EffectDirt))
                    continue;
                if (!board.IsOpenAboveForGrass(x, y))
                    continue;
                if (board.IsSulfurAlreadyDevouredCell(x, y))
                    continue;

                long key = TetrisBoard.MakeCellKey(x, y);
                _snowGrassEligibleScratch.Add(key);

                if (_snowGrassReady.Contains(key) || _snowGrassPending.ContainsKey(key))
                    continue;

                _snowGrassPending[key] = RollDelay(snowGrassDelayMin, snowGrassDelayMax);
            }
        }

        // 仅取消尚未积雪的等待；已积雪格即使被盖住也保持到雪结束
        _snowCoverScratch.Clear();
        foreach (long key in _snowGrassPending.Keys)
        {
            if (!_snowGrassEligibleScratch.Contains(key))
                _snowCoverScratch.Add(key);
        }

        for (int i = 0; i < _snowCoverScratch.Count; i++)
            _snowGrassPending.Remove(_snowCoverScratch[i]);

        _snowCoverScratch.Clear();
        foreach (var pair in _snowGrassPending)
            _snowCoverScratch.Add(pair.Key);

        float dt = Time.deltaTime;
        for (int i = 0; i < _snowCoverScratch.Count; i++)
        {
            long key = _snowCoverScratch[i];
            float remain = _snowGrassPending[key] - dt;
            if (remain > 0f)
            {
                _snowGrassPending[key] = remain;
                continue;
            }

            _snowGrassPending.Remove(key);
            _snowGrassReady.Add(key);
        }

        PruneInvalidSnowCoverCells();
    }

    private void BeginSnowThawIfNeeded()
    {
        if (_snowThawing)
            return;

        _snowThawing = true;
        _snowGrassPending.Clear();

        foreach (long key in _snowGrassReady)
        {
            if (!_snowThawPending.ContainsKey(key))
                _snowThawPending[key] = RollDelay(snowThawDelayMin, snowThawDelayMax);
        }

        foreach (long key in _snowLeafReady)
        {
            if (!_snowThawPending.ContainsKey(key))
                _snowThawPending[key] = RollDelay(snowThawDelayMin, snowThawDelayMax);
        }
    }

    private void TickSnowThaw()
    {
        if (!_snowThawing)
            return;

        PruneInvalidSnowCoverCells();

        _snowCoverScratch.Clear();
        foreach (var pair in _snowThawPending)
            _snowCoverScratch.Add(pair.Key);

        float dt = Time.deltaTime;
        for (int i = 0; i < _snowCoverScratch.Count; i++)
        {
            long key = _snowCoverScratch[i];
            if (!_snowThawPending.TryGetValue(key, out float remain))
                continue;

            remain -= dt;
            if (remain > 0f)
            {
                _snowThawPending[key] = remain;
                continue;
            }

            _snowThawPending.Remove(key);
            _snowGrassReady.Remove(key);
            _snowLeafReady.Remove(key);

            TetrisBoard.UnpackCellKey(key, out int x, out int y);
            board.RestoreSnowCoverCellVisual(x, y);
        }
    }

    private void PruneInvalidSnowCoverCells()
    {
        if (board == null)
            return;

        PruneReadySet(_snowGrassReady, PieceShape.EffectDirt);
        PruneSnowLeafReadySet();

        _snowCoverScratch.Clear();
        foreach (long key in _snowThawPending.Keys)
        {
            if (_snowGrassReady.Contains(key) || _snowLeafReady.Contains(key))
                continue;
            _snowCoverScratch.Add(key);
        }

        for (int i = 0; i < _snowCoverScratch.Count; i++)
            _snowThawPending.Remove(_snowCoverScratch[i]);
    }

    private void PruneSnowLeafReadySet()
    {
        _snowCoverScratch.Clear();
        foreach (long key in _snowLeafReady)
        {
            TetrisBoard.UnpackCellKey(key, out int x, out int y);
            if (!board.IsSnowCoverableLeafCell(x, y))
                _snowCoverScratch.Add(key);
        }

        for (int i = 0; i < _snowCoverScratch.Count; i++)
        {
            long key = _snowCoverScratch[i];
            _snowLeafReady.Remove(key);
            TetrisBoard.UnpackCellKey(key, out int x, out int y);
            if (board.IsInside(x, y))
                board.RestoreSnowCoverCellVisual(x, y);
        }
    }

    private void PruneReadySet(HashSet<long> ready, string effectId)
    {
        _snowCoverScratch.Clear();
        foreach (long key in ready)
        {
            TetrisBoard.UnpackCellKey(key, out int x, out int y);
            if (!board.IsInside(x, y) ||
                board.IsSulfurAlreadyDevouredCell(x, y) ||
                !board.HasEffectTag(x, y, effectId))
                _snowCoverScratch.Add(key);
        }

        for (int i = 0; i < _snowCoverScratch.Count; i++)
            ready.Remove(_snowCoverScratch[i]);
    }

    private static float RollDelay(float min, float max)
    {
        min = Mathf.Max(0f, min);
        max = Mathf.Max(min, max);
        return Random.Range(min, max);
    }

    private void ForceClearSnowCover()
    {
        if (board != null && (_snowCoverApplied || _snowGrassReady.Count > 0 || _snowLeafReady.Count > 0))
            board.ClearSnowCoverVisuals();

        _snowCoverApplied = false;
        _snowThawing = false;
        _snowGrassPending.Clear();
        _snowGrassReady.Clear();
        _snowLeafReady.Clear();
        _snowThawPending.Clear();
    }

    private void TickFreeze()
    {
        if (!freezeEnabled || iceSprite == null || !IsVisuallySnowing)
        {
            _freezeScanRemain = 0f;
            return;
        }

        ResolveBoard();
        BindBoardEvents();

        if (_freezeSuppressRemain > 0f)
        {
            _freezeSuppressRemain -= Time.deltaTime;
            _freezeScanRemain = 0f;
            return;
        }

        _freezeScanRemain -= Time.deltaTime;
        if (_freezeScanRemain > 0f)
            return;

        _freezeScanRemain = freezeScanInterval;
        if (board == null)
            return;

        if (!board.ProcessSnowFreezeTopPoolWater(iceSprite))
            return;

        ApplyFreezeBoardChanges();
    }

    private void BindBoardEvents()
    {
        if (board == _subscribedBoard)
            return;

        UnbindBoardEvents();
        if (board == null)
            return;

        board.FluidPieceLocked += OnFluidPieceLocked;
        _subscribedBoard = board;
    }

    private void UnbindBoardEvents()
    {
        if (_subscribedBoard == null)
            return;

        _subscribedBoard.FluidPieceLocked -= OnFluidPieceLocked;
        _subscribedBoard = null;
    }

    private void OnFluidPieceLocked(FluidPieceLockRecord record)
    {
        if (record.Kind != FluidKind.Water)
            return;

        _freezeSuppressRemain = freezeSuppressAfterWaterLock;
    }

    private void ApplyFreezeBoardChanges()
    {
        if (board == null)
            return;

        GameController game = Object.FindObjectOfType<GameController>();
        if (game != null)
            game.ClearFullLinesWithRewards();
        else if (board.ClearFullLines(out bool clearedUniqueRow) > 0 && clearedUniqueRow)
            AchievementSystem.Instance?.NotifyUniqueLineCleared();

        board.FinishBatchBoardEdit();

        FluidRuntime fluid = FluidRuntime.Find(board);
        if (fluid == null)
            return;

        fluid.EnqueueUnsettledFluid(FluidKind.Water);
        fluid.EnqueueUnsettledFluid(FluidKind.Lava);
    }

    private void ResolveBoard()
    {
        if (board != null)
            return;

        ResolveBorder(boardBorder);
        if (boardBorder != null)
            board = boardBorder.GetComponent<TetrisBoard>();
        if (board == null)
            board = GetComponent<TetrisBoard>();
        if (board == null)
            board = FindObjectOfType<TetrisBoard>();
    }

    private void EnsureCycleStarted()
    {
        if (_cycleInited)
            return;
        _cycleInited = true;
        _wantSnow = false;
        _timeRemaining = RollDurationSeconds(snowing: false);
    }

    private void TickCycle()
    {
        if (!cycleEnabled || _cycleSuppressedByExclusive || forceSnow)
            return;

        EnsureCycleStarted();
        _timeRemaining -= Time.deltaTime;
        if (_timeRemaining > 0f)
            return;

        _wantSnow = !_wantSnow;
        _timeRemaining = RollDurationSeconds(_wantSnow);
    }

    private float RollDurationSeconds(bool snowing)
    {
        float min = snowing ? snowDurationMin : clearDurationMin;
        float max = snowing
            ? Mathf.Max(snowDurationMin, snowDurationMax)
            : Mathf.Max(clearDurationMin, clearDurationMax);
        return Random.Range(min, max);
    }

    private void EnsureVisual()
    {
        if (snowVisual != null)
            return;

        ResolveBorder(boardBorder);
        GameObject host = boardBorder != null ? boardBorder.gameObject : gameObject;
        snowVisual = GetComponent<BoardSnowVisual>();
        if (snowVisual == null && boardBorder != null)
            snowVisual = boardBorder.GetComponent<BoardSnowVisual>();
        if (snowVisual == null)
            snowVisual = FindObjectOfType<BoardSnowVisual>();
        if (snowVisual == null)
        {
            snowVisual = host.GetComponent<BoardSnowVisual>();
            if (snowVisual == null)
                snowVisual = host.AddComponent<BoardSnowVisual>();
        }
    }
}
