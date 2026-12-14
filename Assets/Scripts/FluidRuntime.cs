using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 棋盘流体运行时：按 FluidKind 管理独立模拟器（水、熔岩）。
/// </summary>
[AddComponentMenu("Tetris/Fluid Runtime")]
public class FluidRuntime : MonoBehaviour
{
    private const int DefaultMaxSimulationTicksPerFrame = 4;

    [Header("调度")]
    [ChineseLabel("流体检查频率(Hz)")]
    [Tooltip("每秒多少次模拟 tick；越低越慢（建议 8~15）。")]
    [SerializeField, Min(1f)] private float fluidSimulationHz = 20f;

    [ChineseLabel("每检查步所需 tick 数")]
    [Tooltip("越大越慢（2 = 实际模拟频率减半）。")]
    [SerializeField, Min(1)] private int ticksPerSimulationStep = 1;

    [ChineseLabel("每帧最多检查 tick 数")]
    [SerializeField, Min(1)] private int maxSimulationTicksPerFrame = DefaultMaxSimulationTicksPerFrame;

    [Header("流动量（全局，不读水/熔岩效果资源）")]
    [ChineseLabel("每步流动量")]
    [Tooltip("单步转移液量；覆盖 Water/Lava 效果 asset 中的同名项。")]
    [SerializeField, Min(1)] private int flowAmountPerStep = 8;

    [ChineseLabel("每 tick 模拟步数")]
    [Tooltip("每个模拟 tick 从队列处理多少格；覆盖效果 asset。")]
    [SerializeField, Min(1)] private int stepsPerTick = 2;

    [Header("模拟强度")]
    [ChineseLabel("队列模拟轮数")]
    [Tooltip("每 tick 最多跑几轮队列。")]
    [SerializeField, Min(1)] private int queuePassCount = 2;

    [ChineseLabel("每 tick 瞬间铺平")]
    [Tooltip("关闭后池面仅靠逐步横流铺平，流动观感更慢、更均匀。")]
    [SerializeField] private bool instantPoolFlattenPerTick;

    private TetrisBoard _board;
    private float _simAccumulator;
    private readonly Dictionary<FluidKind, FluidSimulator> _simulators = new Dictionary<FluidKind, FluidSimulator>();
    private readonly Dictionary<FluidKind, IFluidEffectConfig> _effectConfigs = new Dictionary<FluidKind, IFluidEffectConfig>();
    private readonly Dictionary<FluidKind, int> _simTickAccumulator = new Dictionary<FluidKind, int>();
    private readonly List<FluidKind> _kindScratch = new List<FluidKind>();

    public bool IsAnySimulating
    {
        get
        {
            foreach (FluidSimulator simulator in _simulators.Values)
            {
                if (simulator.IsSimulating || simulator.IsFlowInProgress)
                    return true;
            }

            return false;
        }
    }

    /// <summary>棋盘上是否有流体仍在流动（模拟队列/下落动画）。</summary>
    public bool IsAnyFluidFlowing()
    {
        if (_fallVisual != null && _fallVisual.HasAnyActiveFalls())
            return true;

        return IsAnySimulating;
    }

    /// <summary>
    /// 该格是否「停稳满液」：液量 ≥ FullLineClearMin，本格无需继续模拟，且无飞向本格的下落动画。
    /// 消行按格判定；对流体用加强停稳检测，避免未稳满液误消行/误播音效。
    /// </summary>
    public bool IsCellFluidSettledForLineClear(FluidKind kind, int x, int y)
    {
        if (_board == null || !_board.IsInside(x, y))
            return false;

        if (_board.GetFluidAmount(kind, x, y) < FluidConstants.FullLineClearMin)
            return false;

        if (GetHiddenFallAmount(kind, x, y) > 0)
            return false;

        if (!_simulators.TryGetValue(kind, out FluidSimulator simulator) || simulator == null)
            return true;

        return simulator.CellIsSettledForLineClear(x, y);
    }

    public void InstantSettleAll()
    {
        FallVisual.CompleteAllImmediately();
        foreach (FluidSimulator simulator in _simulators.Values)
            simulator.InstantSettleAll();

        if (_board == null)
            return;

        _board.RefreshAllFluidVisuals(FluidKind.Water);
        _board.RefreshAllFluidVisuals(FluidKind.Lava);
    }

    public void InstantSettleAll(FluidKind kind)
    {
        FallVisual.CompleteAllImmediately();
        EnsureSimulator(kind)?.InstantSettleAll();

        if (_board != null)
            _board.RefreshAllFluidVisuals(kind);
    }

    private FluidFallVisualCoordinator _fallVisual;

    public FluidFallVisualCoordinator FallVisual
    {
        get
        {
            if (_fallVisual == null)
                _fallVisual = GetComponent<FluidFallVisualCoordinator>();
            if (_fallVisual == null)
                _fallVisual = gameObject.AddComponent<FluidFallVisualCoordinator>();
            if (_board != null)
                _fallVisual.Bind(_board);
            return _fallVisual;
        }
    }

    public int GetHiddenFallAmount(FluidKind kind, int x, int y) =>
        _fallVisual != null ? _fallVisual.GetHiddenFallAmount(kind, x, y) : 0;

    public static FluidRuntime GetOrCreate(TetrisBoard board)
    {
        if (board == null)
            return null;

        var runtime = board.GetComponent<FluidRuntime>();
        if (runtime == null)
            runtime = board.gameObject.AddComponent<FluidRuntime>();
        runtime._board = board;
        return runtime;
    }

    public static FluidRuntime Find(TetrisBoard board)
    {
        if (board == null)
            return null;
        return board.GetComponent<FluidRuntime>();
    }

    public bool HasActiveFallVisuals(FluidKind kind) =>
        _fallVisual != null && _fallVisual.HasActiveFalls(kind);

    /// <summary>棋盘上是否仍有未停稳流体（任一流体种类或下落动画）。</summary>
    public bool HasAnyUnsettledFluid()
    {
        if (_fallVisual != null && _fallVisual.HasAnyActiveFalls())
            return true;

        foreach (FluidSimulator simulator in _simulators.Values)
        {
            if (simulator != null && simulator.HasUnsettledCells())
                return true;
        }

        return false;
    }

    public bool IsSimulating(FluidKind kind)
    {
        if (_fallVisual != null && _fallVisual.HasActiveFalls(kind))
            return true;

        return _simulators.TryGetValue(kind, out FluidSimulator simulator) &&
               (simulator.IsSimulating || simulator.IsFlowInProgress);
    }

    /// <summary>该格是否仍被流体模拟器标记为需要流动（Debug / 诊断用）。</summary>
    public bool CellNeedsFlowSimulation(FluidKind kind, int x, int y)
    {
        if (_board == null || !_board.IsInside(x, y))
            return false;

        if (_board.GetFluidAmount(kind, x, y) < FluidConstants.MinAmount)
            return false;

        return _simulators.TryGetValue(kind, out FluidSimulator simulator) &&
               simulator.CellNeedsFlowSimulation(x, y);
    }

    public void BindEffect(IFluidEffectConfig config)
    {
        if (config == null)
            return;

        _effectConfigs[config.FluidKind] = config;
        EnsureSimulator(config.FluidKind);
        EnqueueUnsettledFluid(config.FluidKind);
    }

    public void ScanAndStartFalling(FluidKind kind)
    {
        WakeUnsettledFluid(kind);
    }

    /// <summary>棋盘变化后仅唤醒未稳定流体格，不做全盘重扫与瞬间铺平。</summary>
    public void WakeUnsettledFluid(FluidKind kind)
    {
        if (!MoreSettingsStore.FluidFlowEnabled)
            return;

        EnsureSimulator(kind)?.EnqueueUnsettledCells();
    }

    /// <summary>消行/反应等：并入未稳定格，流动进行中也不打断。</summary>
    public void EnqueueUnsettledFluid(FluidKind kind)
    {
        if (!MoreSettingsStore.FluidFlowEnabled)
            return;

        EnsureSimulator(kind)?.EnqueueUnsettledCells();
    }

    public void EnqueueFluidCell(FluidKind kind, int x, int y)
    {
        if (!MoreSettingsStore.FluidFlowEnabled)
            return;

        EnsureSimulator(kind)?.EnqueueFluidCell(x, y);
    }

    /// <summary>下方格液量变化后，唤醒正上方同列流体格（若存在）。</summary>
    public void EnqueueFluidColumnAbove(FluidKind kind, int x, int belowY)
    {
        if (_board == null || !_board.IsInside(x, belowY + 1))
            return;

        EnqueueFluidCell(kind, x, belowY + 1);
    }

    private void Awake()
    {
        if (_board == null)
            _board = GetComponent<TetrisBoard>();
    }

    private void Update()
    {
        if (!MoreSettingsStore.FluidFlowEnabled)
            return;

        if (GameplayClock.Instance != null && GameplayClock.Instance.IsDriving)
            return;

        if (_board == null || _effectConfigs.Count == 0)
            return;

        float hz = Mathf.Max(1f, fluidSimulationHz);
        float tickDuration = 1f / hz;
        _simAccumulator += Time.unscaledDeltaTime;

        int tickCap = Mathf.Max(1, maxSimulationTicksPerFrame);
        int ticks = 0;
        while (_simAccumulator >= tickDuration && ticks < tickCap)
        {
            _simAccumulator -= tickDuration;
            ticks++;
            ProcessSimulationTick();
        }
    }

    /// <summary>统一 tick 驱动：按 fluidSimulationHz 累加后执行流体模拟步。</summary>
    public void SimulationTick(float dt)
    {
        if (!MoreSettingsStore.FluidFlowEnabled)
            return;

        if (_board == null || _effectConfigs.Count == 0)
            return;

        float hz = Mathf.Max(1f, fluidSimulationHz);
        float tickDuration = 1f / hz;
        _simAccumulator += dt;

        int tickCap = Mathf.Max(1, maxSimulationTicksPerFrame);
        int ran = 0;
        while (_simAccumulator >= tickDuration && ran < tickCap)
        {
            _simAccumulator -= tickDuration;
            ProcessSimulationTick();
            ran++;
        }
    }

    private void ProcessSimulationTick()
    {
        // ProcessFrame 可能触发 BoardChanged → BindEffect，不可直接 foreach 字典
        _kindScratch.Clear();
        _kindScratch.AddRange(_effectConfigs.Keys);

        for (int i = 0; i < _kindScratch.Count; i++)
        {
            FluidKind kind = _kindScratch[i];
            if (!_effectConfigs.TryGetValue(kind, out IFluidEffectConfig config) || config == null)
                continue;

            if (!ShouldRunSimulationStep(kind))
                continue;

            FluidSimulator simulator = EnsureSimulator(kind);
            if (simulator == null)
                continue;

            int steps = ResolveStepsPerTick(config);
            simulator.ProcessFrame(
                steps,
                config.FlowRatePerStep,
                ResolveFlowAmountPerStep(config),
                queuePassCount,
                instantPoolFlattenPerTick);
        }

        LavaWaterReactionRuntime.GetOrCreate(_board)?.TickReactionScanIfNeeded();
    }

    private int ResolveStepsPerTick(IFluidEffectConfig config)
    {
        if (stepsPerTick > 0)
            return stepsPerTick;

        return config != null ? config.StepsPerTick : 1;
    }

    private byte ResolveFlowAmountPerStep(IFluidEffectConfig config)
    {
        if (flowAmountPerStep > 0)
            return (byte)Mathf.Clamp(flowAmountPerStep, 1, FluidConstants.MaxAmount);

        if (config != null)
            return config.FlowAmountPerStep;

        return FluidConstants.DefaultFlowAmountPerStep;
    }

    private bool ShouldRunSimulationStep(FluidKind kind)
    {
        int required = Mathf.Max(1, ticksPerSimulationStep);
        if (!_simTickAccumulator.TryGetValue(kind, out int accumulated))
            accumulated = 0;

        accumulated++;
        if (accumulated < required)
        {
            _simTickAccumulator[kind] = accumulated;
            return false;
        }

        _simTickAccumulator[kind] = 0;
        return true;
    }

    private void LateUpdate()
    {
        if (GameplayClock.Instance != null && GameplayClock.Instance.IsDriving)
            return;

        PostBoardTick();
    }

    public void PostBoardTick()
    {
        _kindScratch.Clear();
        _kindScratch.AddRange(_simulators.Keys);

        for (int i = 0; i < _kindScratch.Count; i++)
        {
            if (!_simulators.TryGetValue(_kindScratch[i], out FluidSimulator simulator) || simulator == null)
                continue;

            simulator.LateUpdateScan();
        }
    }

    private FluidSimulator EnsureSimulator(FluidKind kind)
    {
        if (_board == null)
            return null;

        if (_simulators.TryGetValue(kind, out FluidSimulator existing))
            return existing;

        bool clearLines = kind == FluidKind.Water || kind == FluidKind.Lava;
        var simulator = new FluidSimulator(_board, kind, clearLines);
        _simulators[kind] = simulator;
        return simulator;
    }
}
