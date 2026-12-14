using System.Collections.Generic;
using System.Text;
using UnityEngine;

/// <summary>
/// 持续监控场上液体：总量变化、锁定流体形状、格级 diff（Console Debug.Log）。
/// </summary>
[AddComponentMenu("Tetris/Fluid Board Debug")]
[DisallowMultipleComponent]
public sealed class FluidBoardDebug : MonoBehaviour
{
    [Header("开关")]
    [ChineseLabel("启用")]
    [SerializeField] private bool debugEnabled = true;

    [Header("持续输出")]
    [ChineseLabel("持续输出")]
    [Tooltip("仅在总量变化或锁定形状时输出一行；流动中的格间转移不再每帧刷屏。")]
    [SerializeField] private bool continuousLog = true;

    [ChineseLabel("仅总量变化时输出格明细")]
    [SerializeField] private bool gridDiffOnlyOnTotalChange = true;

    [ChineseLabel("周期性摘要(秒)")]
    [Tooltip("0=关闭。流动中每隔 N 秒输出一行盘面摘要（不含格明细）。")]
    [SerializeField, Min(0f)] private float periodicSummarySeconds = 2f;

    [ChineseLabel("变化时输出完整快照")]
    [SerializeField] private bool fullSnapshotOnChange;

    [ChineseLabel("记录锁定流体形状")]
    [SerializeField] private bool logFluidPieceLock = true;

    [Header("定时/按键(可选)")]
    [ChineseLabel("定时完整快照")]
    [SerializeField] private bool autoLog;

    [ChineseLabel("定时间隔(秒)")]
    [SerializeField, Min(0.1f)] private float autoLogIntervalSeconds = 2f;

    [ChineseLabel("按键完整快照")]
    [SerializeField] private bool logOnKey = true;

    [ChineseLabel("快捷键")]
    [SerializeField] private KeyCode logKey = KeyCode.F9;

    [Header("内容")]
    [ChineseLabel("列出每格明细")]
    [SerializeField] private bool listEachFluidCell = true;

    [ChineseLabel("按行汇总")]
    [SerializeField] private bool includeRowTotals = true;

    [ChineseLabel("对比上次快照")]
    [SerializeField] private bool compareWithLastSnapshot = true;

    private TetrisBoard _board;
    private FluidRuntime _fluid;
    private float _autoAccum;
    private int _changeSeq;
    private float _playStartTime;

    private int _lastWaterTotal = -1;
    private int _lastLavaTotal = -1;
    private int _lastWaterCells = -1;
    private int _lastLavaCells = -1;
    private int _baselineWater = -1;
    private int _baselineLava = -1;

    private int _sessionLockWater;
    private int _sessionLockLava;
    private int _sessionLockCount;
    private int _sessionBoardLossWater;
    private int _sessionBoardLossLava;

    private float _summaryAccum;
    private int _snapW;
    private int _snapH;
    private byte[] _snapWater;
    private byte[] _snapLava;
    private bool _hasSnap;
    private bool _subscribed;

    /// <summary>棋盘上无则添加并启用持续监控（进入游戏一键挂载用）。</summary>
    public static FluidBoardDebug EnsureOnBoard(TetrisBoard board)
    {
        if (board == null)
            return null;

#if !UNITY_EDITOR && !DEVELOPMENT_BUILD
        return board.GetComponent<FluidBoardDebug>();
#endif

        var existing = board.GetComponent<FluidBoardDebug>();
        if (existing != null)
            return existing;

        var debug = board.gameObject.AddComponent<FluidBoardDebug>();
        debug.ConfigureContinuousDefaults();
        Debug.Log("[FluidDebug] 已挂载：仅总量变化/锁定时输出；F9=完整快照；每2s流动摘要。", board);
        return debug;
    }

    public void ConfigureContinuousDefaults()
    {
        continuousLog = true;
        logFluidPieceLock = true;
        gridDiffOnlyOnTotalChange = true;
        periodicSummarySeconds = 2f;
        compareWithLastSnapshot = true;
        fullSnapshotOnChange = false;
        listEachFluidCell = false;
    }

    private void Awake()
    {
        _board = GetComponent<TetrisBoard>();
        if (_board == null)
            _board = FindObjectOfType<TetrisBoard>();
#if !UNITY_EDITOR && !DEVELOPMENT_BUILD
        debugEnabled = false;
        enabled = false;
#endif
    }

    private void OnEnable()
    {
        _playStartTime = Time.unscaledTime;
        TrySubscribe();
    }

    private void OnDisable() => Unsubscribe();

    private void Update()
    {
        if (!debugEnabled || !Application.isPlaying)
            return;

        EnsureRefs();
        TrySubscribe();

        if (logOnKey && Input.GetKeyDown(logKey))
            LogFullSnapshot("按键");

        if (autoLog)
        {
            _autoAccum += Time.unscaledDeltaTime;
            if (_autoAccum >= autoLogIntervalSeconds)
            {
                _autoAccum = 0f;
                LogFullSnapshot("定时");
            }
        }
    }

    private void LateUpdate()
    {
        if (!debugEnabled || !Application.isPlaying || !continuousLog)
            return;

        EnsureRefs();
        if (_board == null)
            return;

        PollContinuousChanges();
    }

    private void TrySubscribe()
    {
        if (_subscribed || _board == null)
            return;

        _board.FluidPieceLocked += OnFluidPieceLocked;
        _board.BoardChanged += OnBoardChanged;
        _subscribed = true;

        if (_baselineWater < 0)
            ResetBaselineFromBoard();
    }

    private void Unsubscribe()
    {
        if (!_subscribed || _board == null)
            return;

        _board.FluidPieceLocked -= OnFluidPieceLocked;
        _board.BoardChanged -= OnBoardChanged;
        _subscribed = false;
    }

    private void OnBoardChanged(TetrisBoard _)
    {
        if (!debugEnabled || !continuousLog)
            return;

        PollContinuousChanges(reason: "棋盘变更");
    }

    private void OnFluidPieceLocked(FluidPieceLockRecord record)
    {
        if (!debugEnabled || !logFluidPieceLock)
            return;

        if (record.Kind == FluidKind.Water)
            _sessionLockWater += record.AmountAdded;
        else if (record.Kind == FluidKind.Lava)
            _sessionLockLava += record.AmountAdded;

        _sessionLockCount++;

        string kindLabel = record.Kind == FluidKind.Water ? "水" : "熔岩";
        Debug.Log(
            $"[FluidDebug] ★锁定流体形状 #{_sessionLockCount} | {kindLabel} " +
            $"原点({record.OriginX},{record.OriginY}) +{record.CellsAdded}格 +{record.AmountAdded}液量" +
            (string.IsNullOrEmpty(record.ShapeEffectId) ? string.Empty : $" | effect={record.ShapeEffectId}"),
            this);

        PollContinuousChanges(forceLog: true, reason: "锁定形状");
    }

    private void PollContinuousChanges(bool forceLog = false, string reason = null)
    {
        if (!TryReadTotals(out int waterTotal, out int waterCells, out int lavaTotal, out int lavaCells))
            return;

        if (_baselineWater < 0)
            ResetBaselineFromBoard();

        bool waterTotalChanged = _lastWaterTotal >= 0 && waterTotal != _lastWaterTotal;
        bool lavaTotalChanged = _lastLavaTotal >= 0 && lavaTotal != _lastLavaTotal;
        bool totalsChanged = waterTotalChanged || lavaTotalChanged;
        bool firstSample = _lastWaterTotal < 0;

        if (waterTotalChanged && waterTotal < _lastWaterTotal)
            _sessionBoardLossWater += _lastWaterTotal - waterTotal;
        if (lavaTotalChanged && lavaTotal < _lastLavaTotal)
            _sessionBoardLossLava += _lastLavaTotal - lavaTotal;

        if (periodicSummarySeconds > 0f)
        {
            _summaryAccum += Time.unscaledDeltaTime;
            if (_summaryAccum >= periodicSummarySeconds)
            {
                _summaryAccum = 0f;
                LogPeriodicSummary(waterTotal, lavaTotal, waterCells, lavaCells);
            }
        }

        if (!forceLog && !firstSample && !totalsChanged)
            return;

        _changeSeq++;
        float t = Time.unscaledTime - _playStartTime;

        var sb = new StringBuilder(320);
        sb.Append("[FluidDebug] #").Append(_changeSeq);
        sb.Append(" t=").Append(t.ToString("F2")).Append('s');
        if (!string.IsNullOrEmpty(reason))
            sb.Append(" [").Append(reason).Append(']');

        AppendTotalDelta(sb, "水", _lastWaterTotal, waterTotal, _baselineWater, waterCells, _lastWaterCells);
        sb.Append(" | ");
        AppendTotalDelta(sb, "熔岩", _lastLavaTotal, lavaTotal, _baselineLava, lavaCells, _lastLavaCells);

        AppendBalanceLine(sb, waterTotal, lavaTotal);

        if (_fluid != null && (totalsChanged || forceLog || firstSample))
        {
            sb.Append(" | 模拟 水=").Append(_fluid.IsSimulating(FluidKind.Water));
            sb.Append(" 熔岩=").Append(_fluid.IsSimulating(FluidKind.Lava));
            sb.Append(" 流动=").Append(_fluid.IsAnyFluidFlowing());
        }

        Debug.Log(sb.ToString(), this);

        bool showGridDiff = compareWithLastSnapshot && _hasSnap &&
                            (!gridDiffOnlyOnTotalChange || totalsChanged || forceLog || firstSample);
        if (showGridDiff)
            Debug.Log(BuildDiffOnlyReport(), this);

        if (fullSnapshotOnChange && totalsChanged)
            LogFullSnapshot("总量变化");

        _lastWaterTotal = waterTotal;
        _lastLavaTotal = lavaTotal;
        _lastWaterCells = waterCells;
        _lastLavaCells = lavaCells;
        CaptureSnapshot();
    }

    private void AppendBalanceLine(StringBuilder sb, int waterTotal, int lavaTotal)
    {
        int waterExpected = _baselineWater + _sessionLockWater - _sessionBoardLossWater;
        int lavaExpected = _baselineLava + _sessionLockLava - _sessionBoardLossLava;

        sb.Append(" | 平衡 水 盘面=").Append(waterTotal);
        sb.Append(" 锁定=").Append(_sessionLockWater);
        if (_sessionLockWater > 0 || _sessionBoardLossWater > 0 || waterTotal != _baselineWater)
            sb.Append(" 守恒差=").Append(waterTotal - waterExpected);

        sb.Append(" | 熔岩 盘面=").Append(lavaTotal);
        sb.Append(" 锁定=").Append(_sessionLockLava);
        sb.Append(" 守恒差=").Append(lavaTotal - lavaExpected);

        if (_sessionBoardLossWater > 0 || _sessionBoardLossLava > 0)
        {
            sb.Append(" | 累计盘面减少 水=").Append(_sessionBoardLossWater);
            sb.Append(" 熔岩=").Append(_sessionBoardLossLava);
            sb.Append(" (反应/消行/清除等，非格间转移)");
        }
    }

    private void LogPeriodicSummary(int waterTotal, int lavaTotal, int waterCells, int lavaCells)
    {
        float t = Time.unscaledTime - _playStartTime;
        var sb = new StringBuilder(200);
        sb.Append("[FluidDebug] …摘要 t=").Append(t.ToString("F1")).Append("s");
        sb.Append(" 水=").Append(waterTotal).Append('(').Append(waterCells).Append("格)");
        sb.Append(" 熔岩=").Append(lavaTotal).Append('(').Append(lavaCells).Append("格)");
        sb.Append(" 锁定+水=").Append(_sessionLockWater).Append(" +熔岩=").Append(_sessionLockLava);
        sb.Append(" 盘面减少 水=").Append(_sessionBoardLossWater).Append(" 熔岩=").Append(_sessionBoardLossLava);
        if (_fluid != null)
            sb.Append(" 流动=").Append(_fluid.IsAnyFluidFlowing());
        Debug.Log(sb.ToString(), this);
    }

    private void AppendTotalDelta(
        StringBuilder sb,
        string label,
        int last,
        int now,
        int baseline,
        int cells,
        int lastCells)
    {
        sb.Append(' ').Append(label).Append(' ');
        if (last >= 0)
            sb.Append(last).Append("→");
        sb.Append(now);

        if (last >= 0 && now != last)
            sb.Append(" (Δ").Append(now - last >= 0 ? "+" : string.Empty).Append(now - last).Append(')');

        if (baseline >= 0 && now != baseline)
            sb.Append(" [较开局").Append(now - baseline >= 0 ? "+" : string.Empty).Append(now - baseline).Append(']');

        if (lastCells >= 0 && cells != lastCells)
            sb.Append(" 格").Append(lastCells).Append("→").Append(cells);
        else
            sb.Append(" 格").Append(cells);
    }

    private void LogFullSnapshot(string trigger)
    {
        if (!debugEnabled)
            return;

        EnsureRefs();
        if (_board == null)
        {
            Debug.LogWarning("[FluidDebug] 未找到 TetrisBoard。", this);
            return;
        }

        Debug.Log($"[FluidDebug] ── 完整快照 ({trigger}) ──\n{BuildFullReport()}", this);
    }

    [ContextMenu("输出完整快照")]
    public void LogFluidState() => LogFullSnapshot("菜单");

    public string BuildReport() => BuildFullReport();

    private string BuildFullReport()
    {
        EnsureRefs();
        var sb = new StringBuilder(512);
        sb.AppendLine("[FluidDebug] 场上液体快照");

        if (_board == null || _board.Width <= 0 || _board.Height <= 0)
        {
            sb.Append("  棋盘未就绪");
            return sb.ToString();
        }

        AppendKindSummary(sb, FluidKind.Water, "水");
        AppendKindSummary(sb, FluidKind.Lava, "熔岩");

        sb.Append("  累计锁定注入: 水=").Append(_sessionLockWater);
        sb.Append(" 熔岩=").Append(_sessionLockLava);
        sb.Append(" 次数=").Append(_sessionLockCount);
        sb.AppendLine();

        if (_fluid != null)
        {
            sb.Append("  运行时: ");
            sb.Append($"模拟中 水={_fluid.IsSimulating(FluidKind.Water)} 熔岩={_fluid.IsSimulating(FluidKind.Lava)}");
            sb.Append($" | 下落动画={_fluid.IsAnyFluidFlowing()}");
            sb.Append($" | 全盘未停稳={_fluid.HasAnyUnsettledFluid()}");
            sb.AppendLine();
        }

        if (compareWithLastSnapshot && _hasSnap)
            AppendSnapshotDiff(sb);

        if (includeRowTotals)
        {
            AppendRowTotals(sb, FluidKind.Water, "水");
            AppendRowTotals(sb, FluidKind.Lava, "熔岩");
        }

        if (listEachFluidCell)
        {
            AppendCellDetails(sb, FluidKind.Water, "水");
            AppendCellDetails(sb, FluidKind.Lava, "熔岩");
        }

        CaptureSnapshot();
        return sb.ToString().TrimEnd();
    }

    private string BuildDiffOnlyReport()
    {
        var sb = new StringBuilder(128);
        sb.AppendLine("[FluidDebug] 格变化明细");
        AppendSnapshotDiff(sb);
        return sb.ToString().TrimEnd();
    }

    [ContextMenu("清除对比基准")]
    public void ClearSnapshotBaseline()
    {
        _hasSnap = false;
        _snapWater = null;
        _snapLava = null;
        _lastWaterTotal = -1;
        _lastLavaTotal = -1;
        _lastWaterCells = -1;
        _lastLavaCells = -1;
        ResetBaselineFromBoard();
    }

    [ContextMenu("重置累计锁定统计")]
    public void ResetLockSessionStats()
    {
        _sessionLockWater = 0;
        _sessionLockLava = 0;
        _sessionLockCount = 0;
        _sessionBoardLossWater = 0;
        _sessionBoardLossLava = 0;
    }

    private void ResetBaselineFromBoard()
    {
        if (TryReadTotals(out int w, out _, out int l, out _))
        {
            _baselineWater = w;
            _baselineLava = l;
        }
    }

    private bool TryReadTotals(
        out int waterTotal,
        out int waterCells,
        out int lavaTotal,
        out int lavaCells)
    {
        waterTotal = waterCells = lavaTotal = lavaCells = 0;
        if (_board == null || _board.Width <= 0 || _board.Height <= 0)
            return false;

        int w = _board.Width;
        int h = _board.Height;
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                byte wa = _board.GetFluidAmount(FluidKind.Water, x, y);
                if (wa >= FluidConstants.MinAmount)
                {
                    waterTotal += wa;
                    waterCells++;
                }

                byte la = _board.GetFluidAmount(FluidKind.Lava, x, y);
                if (la >= FluidConstants.MinAmount)
                {
                    lavaTotal += la;
                    lavaCells++;
                }
            }
        }

        return true;
    }

    private bool HasGridDiff(int waterTotal, int lavaTotal)
    {
        if (!_hasSnap || _board == null)
            return false;

        if (_board.Width != _snapW || _board.Height != _snapH)
            return true;

        int w = _board.Width;
        int h = _board.Height;
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                int i = x + y * w;
                if (_board.GetFluidAmount(FluidKind.Water, x, y) != _snapWater[i])
                    return true;
                if (_board.GetFluidAmount(FluidKind.Lava, x, y) != _snapLava[i])
                    return true;
            }
        }

        return false;
    }

    private void CaptureSnapshot()
    {
        if (_board == null)
            return;

        int w = _board.Width;
        int h = _board.Height;
        if (w <= 0 || h <= 0)
            return;

        int n = w * h;
        if (_snapWater == null || _snapW != w || _snapH != h)
        {
            _snapWater = new byte[n];
            _snapLava = new byte[n];
            _snapW = w;
            _snapH = h;
        }

        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                int i = x + y * w;
                _snapWater[i] = _board.GetFluidAmount(FluidKind.Water, x, y);
                _snapLava[i] = _board.GetFluidAmount(FluidKind.Lava, x, y);
            }
        }

        _hasSnap = true;
    }

    private void AppendSnapshotDiff(StringBuilder sb)
    {
        int w = _board.Width;
        int h = _board.Height;
        if (w != _snapW || h != _snapH)
        {
            sb.AppendLine("  对比: 棋盘尺寸变化，跳过");
            return;
        }

        AppendKindDiff(sb, FluidKind.Water, "水", _snapWater);
        AppendKindDiff(sb, FluidKind.Lava, "熔岩", _snapLava);
    }

    private void AppendKindDiff(StringBuilder sb, FluidKind kind, string label, byte[] prev)
    {
        int w = _board.Width;
        int h = _board.Height;
        int prevTotal = 0;
        int nowTotal = 0;
        int prevCells = 0;
        int nowCells = 0;

        var cleared = new List<string>(8);
        var appeared = new List<string>(8);
        var changed = new List<string>(8);

        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                int i = x + y * w;
                byte was = prev[i];
                byte now = _board.GetFluidAmount(kind, x, y);

                if (was >= FluidConstants.MinAmount)
                {
                    prevTotal += was;
                    prevCells++;
                }

                if (now >= FluidConstants.MinAmount)
                {
                    nowTotal += now;
                    nowCells++;
                }

                bool had = was >= FluidConstants.MinAmount;
                bool has = now >= FluidConstants.MinAmount;
                if (had && !has)
                    cleared.Add($"({x},{y}) 原={was}");
                else if (!had && has)
                    appeared.Add($"({x},{y}) 现={now}");
                else if (had && has && was != now)
                    changed.Add($"({x},{y}) {was}->{now} ({now - was:+0;-0;0})");
            }
        }

        if (cleared.Count == 0 && appeared.Count == 0 && changed.Count == 0 &&
            prevTotal == nowTotal && prevCells == nowCells)
            return;

        sb.Append("  对比 ").Append(label).Append(": ");
        sb.Append($"总量 {prevTotal}->{nowTotal} ({nowTotal - prevTotal:+0;-0;0})");
        sb.Append($" | 格数 {prevCells}->{nowCells}");
        sb.AppendLine();

        if (cleared.Count > 0 && nowTotal == prevTotal && nowTotal > 0)
            sb.AppendLine("    ※ 格变空但总量不变 → 液体转移（竖落/横流/铺平）");

        if (nowTotal != prevTotal)
            sb.AppendLine($"    ※ 总量变化 {nowTotal - prevTotal:+0;-0;0} → 反应/消行/清除/挤开溢出（非格间转移）");

        AppendDiffList(sb, "变空", cleared, 12);
        AppendDiffList(sb, "新增", appeared, 12);
        AppendDiffList(sb, "变化", changed, 16);
    }

    private static void AppendDiffList(StringBuilder sb, string title, List<string> items, int maxLines)
    {
        if (items.Count == 0)
            return;

        sb.Append("    ").Append(title).Append('(').Append(items.Count).Append("): ");
        int show = Mathf.Min(items.Count, maxLines);
        for (int i = 0; i < show; i++)
        {
            if (i > 0)
                sb.Append(", ");
            sb.Append(items[i]);
        }

        if (items.Count > show)
            sb.Append(" …(+").Append(items.Count - show).Append(')');

        sb.AppendLine();
    }

    private void EnsureRefs()
    {
        if (_board == null)
            _board = GetComponent<TetrisBoard>();
        if (_board == null)
            _board = FindObjectOfType<TetrisBoard>();
        if (_board != null)
            _fluid = FluidRuntime.Find(_board);
    }

    private void AppendKindSummary(StringBuilder sb, FluidKind kind, string label)
    {
        int w = _board.Width;
        int h = _board.Height;
        int cellCount = 0;
        int total = 0;
        int unsettled = 0;
        int hiddenFall = 0;

        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                byte amount = _board.GetFluidAmount(kind, x, y);
                if (amount < FluidConstants.MinAmount)
                    continue;

                cellCount++;
                total += amount;

                if (_fluid != null && _fluid.CellNeedsFlowSimulation(kind, x, y))
                    unsettled++;

                if (_fluid != null)
                    hiddenFall += _fluid.GetHiddenFallAmount(kind, x, y);
            }
        }

        sb.Append("  ").Append(label).Append(": ");
        sb.Append($"总量={total} 格数={cellCount} 待模拟={unsettled}");
        if (hiddenFall > 0)
            sb.Append($" 飞向本格(动画)={hiddenFall}");
        sb.AppendLine();
    }

    private void AppendRowTotals(StringBuilder sb, FluidKind kind, string label)
    {
        int w = _board.Width;
        int h = _board.Height;
        bool any = false;

        for (int y = 0; y < h; y++)
        {
            int rowTotal = 0;
            int rowCells = 0;
            for (int x = 0; x < w; x++)
            {
                byte amount = _board.GetFluidAmount(kind, x, y);
                if (amount < FluidConstants.MinAmount)
                    continue;

                rowTotal += amount;
                rowCells++;
            }

            if (rowCells == 0)
                continue;

            if (!any)
            {
                sb.Append("  ").Append(label).Append(" 按行: ");
                any = true;
            }
            else
            {
                sb.Append(" | ");
            }

            sb.Append('y').Append(y).Append('=').Append(rowTotal);
            sb.Append('(').Append(rowCells).Append('格').Append(')');
        }

        if (any)
            sb.AppendLine();
    }

    private void AppendCellDetails(StringBuilder sb, FluidKind kind, string label)
    {
        int w = _board.Width;
        int h = _board.Height;
        bool header = false;

        for (int y = h - 1; y >= 0; y--)
        {
            for (int x = 0; x < w; x++)
            {
                byte amount = _board.GetFluidAmount(kind, x, y);
                if (amount < FluidConstants.MinAmount)
                    continue;

                if (!header)
                {
                    sb.Append("  ").Append(label).Append(" 明细:");
                    header = true;
                }

                sb.AppendLine();
                sb.Append("    (").Append(x).Append(',').Append(y).Append(") ");
                sb.Append("液量=").Append(amount).Append('/').Append(FluidConstants.MaxAmount);
                sb.Append(' ').Append(DescribeCellKind(kind, x, y));

                if (_fluid != null)
                {
                    if (_fluid.CellNeedsFlowSimulation(kind, x, y))
                        sb.Append(" [待模拟]");
                    else
                        sb.Append(" [停稳]");

                    int incoming = _fluid.GetHiddenFallAmount(kind, x, y);
                    if (incoming > 0)
                        sb.Append(" 下落动画入=").Append(incoming);

                    if (amount >= FluidConstants.FullLineClearMin &&
                        _fluid.IsCellFluidSettledForLineClear(kind, x, y))
                        sb.Append(" [可消行]");
                }

                if (kind == FluidKind.Water)
                {
                    float fill = FluidWaterColumnVisual.GetFill01(_board, x, y);
                    sb.Append(" 渲染fill=").Append(fill.ToString("F2"));
                }
            }
        }

        if (header)
            sb.AppendLine();
    }

    private string DescribeCellKind(FluidKind kind, int x, int y)
    {
        if (_board.IsLeafCell(x, y))
            return "树叶";

        if (kind == FluidKind.Water && _board.IsWaterFilled(x, y))
            return "含水固体";

        if (_board.IsSuspendedPoolFluid(kind, x, y))
            return "悬浮池";

        if (_board.GetFluidFallCapacity(kind, x, y) > 0)
            return "可竖落";

        return "池面";
    }
}
